<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:for-each select="library/book"><xsl:value-of select="concat(position(),'/',last(),' ')"/></xsl:for-each>|<xsl:value-of select="count(//book[@year=2005])"/>|<xsl:value-of select="library/book[last()]/@id"/>|<xsl:value-of select="library/book[position() mod 2 = 0]/@id"/>|<xsl:value-of select="(library/book)[2]/@id"/>|<xsl:value-of select="library/book[1]/following-sibling::book[2]/@id"/>|<xsl:value-of select="library/book[3]/preceding-sibling::book[1]/@id"/></xsl:template>
</xsl:stylesheet>
