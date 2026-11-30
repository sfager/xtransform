<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:value-of select="id('two')"/>|<xsl:value-of select="id('one two')[2]/@id"/>|<xsl:value-of select="id(doc/e[2]/@ref)"/>|<xsl:value-of select="count(id('none'))"/></xsl:template>
</xsl:stylesheet>
