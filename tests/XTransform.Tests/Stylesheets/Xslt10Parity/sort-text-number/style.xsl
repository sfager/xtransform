<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:for-each select="library/book"><xsl:sort select="@year" data-type="number" order="descending"/><xsl:sort select="author"/><xsl:value-of select="concat(@id,' ',@year,' ',author,'&#10;')"/></xsl:for-each>
<xsl:for-each select="library/book"><xsl:sort select="price" data-type="number"/><xsl:value-of select="concat(price,' ')"/></xsl:for-each></xsl:template>
</xsl:stylesheet>
